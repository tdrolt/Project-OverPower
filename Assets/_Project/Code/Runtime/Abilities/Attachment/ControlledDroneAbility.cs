using Photon.Pun;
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
    /// The controlled drone (ControlledDroneRule; an attachment in no kit today): right click launches it from him and for Control Seconds his movement keys fly it at
    /// Fly Speed instead of walking him (he stands, and can be hit), never more than Max Range from where he stands; his view follows it.
    /// It stays inside the arena. His team sees Sight Radius round it while it flies; everyone sees the drone. Left click fires one tag dart a flight from the drone
    /// toward the cursor: the first enemy it reaches is shown to his team for Tag Seconds wherever they go (no damage); walls stop it.
    /// A second right click, the time running out, a stun or his death ends it; the drone falls and the cooldown starts from then.
    /// Networking: the cast's phases (no PhotonView): the launch, each change of his keys (where the drone is and where it heads), the
    /// dart and where it ended, and the end. Every client flies the drone with ControlledDroneRule.PositionAt from the last steer, so it moves
    /// smoothly on every screen. The caster's client alone decides the dart's hit, like every cast.
    /// </summary>
    public sealed class ControlledDroneAbility : AbilityModule
    {
        private const byte PhaseLaunch = 0, PhaseSteer = 1, PhaseDart = 2, PhaseDartEnd = 3, PhaseEnd = 4; // 0 is always the press

        // Not design numbers: steers go out at most this often (a key tap still reaches everyone), and the dart flies at a body's middle.
        private const float SteerSendSeconds = 0.1f;
        private const float BodyMiddle = 1.1f;
        private const float ArenaLookAheadSeconds = 0.15f; // covers the steer send interval, so the drone halts at the edge, not past it
        private const int MaxDartHits = 16;

        [Header("Flight")]
        [SerializeField, Min(0.1f), Tooltip("How long you fly the drone, in seconds. You stand still meanwhile (and can be hit); a second right " +
                 "click ends it sooner.")]
        private float controlSeconds = 5f;

        [SerializeField, Min(0.1f), Tooltip("How fast the drone flies under your movement keys, in metres a second.")]
        private float flySpeed = 12f;

        [SerializeField, Min(1f), Tooltip("How far from you the drone can go, in metres. It stops at this distance however you steer.")]
        private float maxRange = 30f;

        [Header("Sight")]
        [SerializeField, Min(0.5f), Tooltip("How far round the drone your team sees while it flies, in metres. Vision only.")]
        private float sightRadius = 6f;

        [SerializeField, Min(2f), Tooltip("How high the drone looks down from, in metres above the floor. High enough that walls inside the " +
                 "circle hide nothing; lower lets tall walls hide what stands right behind them.")]
        private float sightHeight = 30f;

        [Header("Tag dart")]
        [SerializeField, Min(0.1f), Tooltip("How long the enemy the dart hits stays shown to your team, wherever they go, in seconds. They see a " +
                 "mark over themselves meanwhile.")]
        private float tagSeconds = 4f;

        [SerializeField, Min(1f), Tooltip("How far the dart flies before it gives up, in metres.")]
        private float dartRange = 20f;

        [SerializeField, Min(1f), Tooltip("How fast the dart flies, in metres a second.")]
        private float dartSpeed = 45f;

        [SerializeField, Min(0.01f), Tooltip("How thick the dart is when it decides what it touched, in metres: bigger is easier to land.")]
        private float dartRadius = 0.25f;

        [SerializeField, Tooltip("Which layers can stop the dart or be tagged by it. Walls stop it; you and your team never do.")]
        private LayerMask dartHitMask = ~0;

        // Owner only.
        private bool controlling;
        private float controlStartedAt;
        private bool dartUsed;
        private Vector3 lastSteerSent;
        private float lastSteerSentAt;
        private bool dartFlying;
        private Vector3 dartAt, dartDirection;
        private float dartTravelled;
        private PlayerInputRouter input;
        private readonly RaycastHit[] dartHits = new RaycastHit[MaxDartHits];

        // Every client: this caster's drone while it flies.
        private bool flying;
        private float flightStartedAt;
        private Vector3 leashCentre, steerFrom, steer;
        private float steerStartedAt;
        private ControlledDroneView view;
        private DroneDartView dart;

        public float ControlSeconds => controlSeconds;
        public float FlySpeed => flySpeed;
        public float MaxRange => maxRange;
        public float SightRadius => sightRadius;
        public float TagSeconds => tagSeconds;

        /// <summary>Every client: where the drone is now, over the floor (meaningless when not flying).</summary>
        public Vector3 DronePosition => ControlledDroneRule.PositionAt(steerFrom, steer, flySpeed, Time.time - steerStartedAt, leashCentre, maxRange);

        /// <summary>Every client: the drone is in the air.</summary>
        public bool Flying => flying;

        /// <summary>Owner only: he is flying it (the HUD shows the slot as running).</summary>
        public override bool IsActive => controlling;

        /// <summary>Flying the drone, he neither shoots (his left click is the dart) nor uses another ability.</summary>
        public override bool LocksCaster => controlling;

        // The cooldown runs from the end, so the press spends nothing (End does).
        protected override bool SpendsChargeOnCast => false;

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
        private ArenaLook Look => Theme != null ? Theme.arenaLook : null;

        protected override void OnValidate()
        {
            base.OnValidate();
            controlSeconds = Mathf.Max(0.1f, controlSeconds);
            flySpeed = Mathf.Max(0.1f, flySpeed);
            maxRange = Mathf.Max(1f, maxRange);
        }

        public override void OnEquip()
        {
            if (Owner == null || !Owner.IsMine)
                return;
            input = Owner.Root.GetComponent<PlayerInputRouter>();
            if (input != null)
                input.PrimaryPressed += HandlePrimaryPressed;
        }

        private void OnDestroy()
        {
            if (input != null)
                input.PrimaryPressed -= HandlePrimaryPressed;
            ReleaseControl();
            Land(flying ? DronePosition : Vector3.zero);
            if (dart != null)
                dart.End(dart.transform.position);
        }

        // ---- owner only ---------------------------------------------------------------------------

        /// <summary>A press launches the drone; a press while flying it ends the flight (DroneEnd.PressedAgain).</summary>
        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (controlling)
            {
                if (ControlledDroneRule.Step(true, Time.time - controlStartedAt, controlSeconds, false, true) == DroneEnd.PressedAgain)
                    EndControl();
                return false;
            }

            controlling = true;
            controlStartedAt = Time.time;
            dartUsed = false;
            lastSteerSent = Vector3.zero;
            lastSteerSentAt = Time.time;
            input?.SetMoveTaken(this, true);
            payload = new CastPayload { Origin = ctx.Origin, Point = ctx.Origin };
            return true;
        }

        public override void OwnerTick(float deltaTime, bool held, CastBlock actorBlock)
        {
            if (dartFlying)
                StepDart(deltaTime);
            if (!controlling)
                return;

            bool stunned = Owner.Status != null && Owner.Status.IsStunned;
            bool alive = Owner.Lifecycle == null || Owner.Lifecycle.IsAlive;
            if (ControlledDroneRule.Step(false, Time.time - controlStartedAt, controlSeconds, stunned, alive) != DroneEnd.None)
            {
                EndControl();
                return;
            }

            Vector3 wanted = Owner.Motor != null ? Owner.Motor.SteerInput() : Vector3.zero;
            wanted.y = 0f;
            wanted = Vector3.ClampMagnitude(wanted, 1f);
            Vector3 ahead = DronePosition + wanted * (flySpeed * ArenaLookAheadSeconds);
            wanted = ControlledDroneRule.SteerKept(wanted, ArenaSymmetry.IsInsideArena(ahead, 0f));
            if (ControlledDroneRule.SendsSteer(lastSteerSent, wanted, Time.time - lastSteerSentAt, SteerSendSeconds))
            {
                lastSteerSent = wanted;
                lastSteerSentAt = Time.time;
                SendPhase(PhaseSteer, new CastPayload { Origin = DronePosition, Direction = wanted });
            }

            if (BodyRole.IsLocalHuman(Owner.PhotonView) && CameraTracking.Instance != null)
            {
                ArenaLook look = Look;
                CameraTracking.Instance.SetFocusPoint(DronePosition, look != null ? look.controlledDroneCameraSeconds : 0.35f);
            }
        }

        /// <summary>Died and Unequipped reach every client, Stunned only the owner: his end phase lands the drone everywhere else.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Silenced || reason == InterruptReason.Grounded)
                return;
            if (controlling)
                EndControl();
            else if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
                Land(DronePosition);
        }

        public override void OnRespawned() => dartFlying = false;

        /// <summary>His left click while he flies it (the router's press, a bot's included): one dart toward the cursor.</summary>
        private void HandlePrimaryPressed()
        {
            if (!ControlledDroneRule.MayFireDart(controlling, dartUsed))
                return;
            dartUsed = true;
            CastContext ctx = CurrentContext();
            Vector3 from = DronePosition + Vector3.up * HoverHeight;
            Vector3 toward = ctx.TargetPoint + Vector3.up * BodyMiddle;
            Vector3 direction = toward - from;
            if (direction.sqrMagnitude < 1e-4f)
                direction = ctx.AimDirection;
            direction.Normalize();
            dartFlying = true;
            dartAt = from;
            dartDirection = direction;
            dartTravelled = 0f;
            SendPhase(PhaseDart, new CastPayload { Origin = from, Direction = direction });
        }

        private float HoverHeight
        {
            get
            {
                ArenaLook look = Look;
                return look != null ? look.controlledDroneHoverHeight : 3.2f;
            }
        }

        /// <summary>One frame of the dart on the caster's client: the first thing it touches decides (ControlledDroneRule.Contact).</summary>
        private void StepDart(float deltaTime)
        {
            float step = Mathf.Min(dartSpeed * deltaTime, dartRange - dartTravelled);
            int count = Physics.SphereCastNonAlloc(dartAt, dartRadius, dartDirection, dartHits, Mathf.Max(step, 0.01f),
                                                   HitMasks.StripNonNegotiableLayers(dartHitMask), QueryTriggerInteraction.Ignore);
            System.Array.Sort(dartHits, 0, count, HitDistance.Instance);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = dartHits[i];
                IDamageable body = hit.collider.GetComponentInParent<IDamageable>();
                bool isPlayer = body != null && !(body is IStructure);
                DartContact contact = ControlledDroneRule.Contact(isPlayer, Owner.ActorNumber, Owner.TeamId,
                                                             isPlayer ? body.ActorNumber : -1, isPlayer ? body.TeamId : -1, isPlayer && body.IsAlive);
                if (contact == DartContact.PassesThrough)
                    continue;
                Vector3 at = hit.distance > 0f ? dartAt + dartDirection * hit.distance : dartAt;
                dartFlying = false;
                SendPhase(PhaseDartEnd, new CastPayload { Point = at, IntArg = contact == DartContact.Tags ? body.ActorNumber : -1 });
                return;
            }

            dartAt += dartDirection * step;
            dartTravelled += step;
            if (dartTravelled >= dartRange - 1e-3f)
            {
                dartFlying = false;
                SendPhase(PhaseDartEnd, new CastPayload { Point = dartAt, IntArg = -1 });
            }
        }

        private sealed class HitDistance : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistance Instance = new HitDistance();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        private void EndControl()
        {
            if (!controlling)
                return;
            Vector3 at = DronePosition;
            ReleaseControl();
            SpendCharge();
            SendPhase(PhaseEnd, new CastPayload { Origin = at });
        }

        private void ReleaseControl()
        {
            if (!controlling)
                return;
            controlling = false;
            input?.SetMoveTaken(this, false);
            if (Owner != null && BodyRole.IsLocalHuman(Owner.PhotonView) && CameraTracking.Instance != null)
            {
                ArenaLook look = Look;
                CameraTracking.Instance.SetFocusPoint(null, look != null ? look.controlledDroneCameraSeconds : 0.35f);
            }
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            switch (cast.Phase)
            {
                case PhaseLaunch:
                    Launch(cast);
                    return;
                case PhaseSteer:
                    if (!flying)
                        return;
                    steerFrom = ControlledDroneRule.Leashed(leashCentre, cast.Payload.Origin, maxRange);
                    steer = cast.Payload.Direction;
                    steerStartedAt = Time.time - cast.SecondsLate;
                    return;
                case PhaseDart:
                    FireDartView(cast);
                    return;
                case PhaseDartEnd:
                    EndDart(cast);
                    return;
                case PhaseEnd:
                    if (flying)
                        Land(cast.Payload.Origin);
                    return;
            }
        }

        private void Launch(in CastEvent cast)
        {
            if (flying)
                Land(DronePosition);
            flying = true;
            flightStartedAt = Time.time - cast.SecondsLate;
            leashCentre = cast.Payload.Origin;
            steerFrom = cast.Payload.Point;
            steer = Vector3.zero;
            steerStartedAt = flightStartedAt;
            view = ControlledDroneView.Begin(Theme, Definition.Id, cast.CasterTeam, steerFrom, sightRadius, Owner.Root.transform,
                                        !cast.IsCasterClient, cast.SecondsLate);
            ControlledDroneSight.Track(view.transform, cast.CasterTeam, sightRadius, sightHeight);
        }

        private void Update()
        {
            if (!flying)
                return;
            // Backstop for an end phase that never arrives (the caster left): nothing flies past its time.
            if (Time.time - flightStartedAt > controlSeconds + 1f && !controlling)
            {
                Land(DronePosition);
                return;
            }
            if (view != null)
                view.FlyTo(DronePosition);
        }

        private void Land(Vector3 at)
        {
            if (!flying)
                return;
            flying = false;
            if (view != null)
            {
                ControlledDroneSight.Stop(view.transform);
                view.Fall(at);
                view = null;
            }
        }

        private void FireDartView(in CastEvent cast)
        {
            if (dart != null)
                dart.End(dart.transform.position);
            dart = DroneDartView.Begin(Theme, Definition.Id, cast.CasterTeam, cast.Payload.Origin, cast.Payload.Direction, dartSpeed, dartRange,
                                       cast.SecondsLate);
        }

        /// <summary>Where the dart stopped; a tag shows the enemy to his team for Tag Seconds and marks them for his team and for themselves.</summary>
        private void EndDart(in CastEvent cast)
        {
            if (dart != null)
            {
                dart.End(cast.Payload.Point);
                dart = null;
            }
            int tagged = cast.Payload.IntArg;
            if (tagged < 0)
                return;
            PhotonView body = PlayerLookup.GetPhotonViewFor(tagged);
            if (body == null)
                return;
            float seconds = Mathf.Max(0f, tagSeconds - cast.SecondsLate);
            TeamSight sight = TeamSight.Local;
            bool friendly = sight != null && sight.IsFriendlyTeam(cast.CasterTeam);
            if (friendly)
                sight.Reveal(body, seconds);
            bool localIsTagged = BodyRole.IsLocalHuman(body);
            if (ControlledDroneRule.ShowsTagMark(localIsTagged, friendly))
                DroneTagMarkView.Begin(Theme, Definition.Id, cast.CasterTeam, body.transform, seconds);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Fly it {ShopNumberFormat.Compact(controlSeconds)}s at {ShopNumberFormat.Compact(flySpeed)} m/s, up to {ShopNumberFormat.Compact(maxRange)}m from you",
                                   $"Your team sees {ShopNumberFormat.Compact(sightRadius)}m round it",
                                   $"Left click: one tag dart, shows the enemy {ShopNumberFormat.Compact(tagSeconds)}s");
    }
}
