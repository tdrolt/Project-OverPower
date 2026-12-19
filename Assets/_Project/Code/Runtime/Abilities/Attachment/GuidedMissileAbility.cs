using System;
using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Dominion;
using Overpower.Match;
using Overpower.UI;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Charge Charlie's guided missile. Right click launches a slow missile that turns toward his cursor for Flight Seconds while he walks and
    /// shoots on. His team sees where it flies (MissileSight). It deals no damage: it sticks to the first enemy it touches and opens a weak spot on
    /// the side it came from (WeakSpot), where his team's guns hit harder. Enemies can shoot it down.
    /// Networking: the cast's phases. Charlie's machine (the host for a bot) alone decides where it flies, what it touches and what hull it has
    /// left; every other client flies the same GuidedMissileRule.Advance from the last steer it heard and only waits to be told how it ends.
    /// </summary>
    public sealed class GuidedMissileAbility : AbilityModule
    {
        private const byte PhaseLaunch = 0, PhaseSteer = 1, PhaseStuck = 2, PhaseEnded = 3; // 0 is always the press

        // Not design numbers.
        private const float MaxSecondsLate = 0.5f;    // the server clock can read nonsense just after joining; never catch up more than this
        private const float SilenceSeconds = 1f;      // no word from its owner for this long (he left, the host changed): the copy ends itself
        private const float TouchHoldSeconds = 0.1f;  // a copy that reaches an enemy waits there for the owner's word instead of flying through
        private const float StraightAheadMetres = 20f;
        private const int MaxHits = 16;

        [Header("Flight")]
        [SerializeField, Min(0.1f), Tooltip("How long the missile flies before it runs out, in seconds.")]
        private float flightSeconds = 5f;

        [SerializeField, Min(0.1f), Tooltip("How fast it flies, in metres a second. Heal Herbert's sprint is 7.5, so a runner cannot quite outrun it.")]
        private float flySpeed = 8.5f;

        [SerializeField, Min(1f), Tooltip("How fast it can turn toward your cursor, in degrees a second. Lower makes it easier to dodge with a sharp " +
                 "turn; at 150 it needs a circle of about 3 metres to turn round, so a cursor closer than that beside it makes it circle.")]
        private float turnDegreesPerSecond = 150f;

        [Header("Hull")]
        [SerializeField, Min(1f), Tooltip("How much gun damage shoots it down.")]
        private float hitPoints = 75f;

        [SerializeField, Min(0.05f), Tooltip("How big a target it is for bullets and beams, in metres from its middle: bigger is easier to shoot down.")]
        private float targetRadius = 0.6f;

        [SerializeField, Min(0.05f), Tooltip("How close to an enemy's body it must pass to stick, in metres: bigger is easier to land.")]
        private float stickRadius = 0.5f;

        [SerializeField, Min(0.02f), Tooltip("How fat it is against walls and Cover, in metres. Thin, so it does not snag on corners.")]
        private float wallRadius = 0.15f;

        [Header("Sight")]
        [SerializeField, Range(0f, 1f), Tooltip("How much your team sees from it, as a share of what a player sees: the same cone and circle, this much " +
                 "smaller, pointing the way it flies.")]
        private float sightShare = 0.4f;

        [Header("Weak spot")]
        [SerializeField, Range(1f, 360f), Tooltip("How wide the weak spot is, in degrees round the enemy. It faces the side the missile came from and stays " +
                 "there however the enemy turns.")]
        private float weakSpotDegrees = 30f;

        [SerializeField, Min(0.1f), Tooltip("How long the weak spot stays open, in seconds.")]
        private float weakSpotSeconds = 6f;

        [SerializeField, Min(0f), Tooltip("How much more your team's shots do through the weak spot: 0.1 is 10% more.")]
        private float weakSpotBonus = 0.1f;

        private static readonly Func<Vector3, float> SlowAt = ProjectileSlowZones.MultiplierAt; // Herbert's dome slows it like any projectile
        private static readonly RaycastHit[] Hits = new RaycastHit[MaxHits];

        // Every client: this caster's missile while it flies.
        private GuidedMissileBody body;
        private MissileState state;
        private Vector3 steerPoint;
        private int flight;
        private int lastEnded = -1;
        private float startedAt, heardAt;
        private bool atWall;
        private float heldUntil = float.NegativeInfinity;
        private Vector3 heldAt;

        // Owner only: the hull, and the ghost the others are drawing.
        private CoverDamageState hull;
        private bool hullChanged;
        private MissileState ghost;
        private Vector3 ghostPoint;
        private float sentAt;
        private int sentSide;
        private IDamageable struck;

        /// <summary>This client launched the missile in the air and decides everything about it. Not IsMine: after a host change the new host runs the
        /// bot's body but not a missile the old one launched.</summary>
        public bool Driving { get; private set; }

        /// <summary>Every client: the missile is in the air.</summary>
        public bool Flying => body != null;
        public Vector3 MissilePosition => state.Position;
        public float MissileHeading => state.Heading;

        public float FlightSeconds => flightSeconds;
        public float StickRadius => stickRadius;

        /// <summary>Owner only, for counting how his flights went.</summary>
        public int Launched { get; private set; }
        public int Stuck { get; private set; }
        public int BonusHits { get; private set; }
        public int[] Ended { get; } = new int[5]; // by MissileEnd

        public override bool IsActive => Flying;

        /// <summary>One at a time, even when an item has the next one ready while this one flies.</summary>
        public override bool IsReady => !Flying;

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;

        private void OnDestroy()
        {
            if (body != null)
                body.Finish(false, MissileEnd.Cancelled, true);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (Flying)
                return false;
            payload = new CastPayload { Origin = ctx.Muzzle, Direction = ctx.AimDirection, Point = ctx.TargetPoint, Seed = flight + 1 };
            Launched++;
            return true;
        }

        /// <summary>One frame on the machine that launched it. A stun only takes his hands off it: it flies straight on.</summary>
        private void Drive(float deltaTime)
        {
            bool stunned = Owner.Status != null && Owner.Status.IsStunned;
            steerPoint = stunned || Owner.Aim == null ? state.Position + WeakSpotRule.Along(state.Heading) * StraightAheadMetres
                                                      : Owner.Aim.GroundPointUnderCursor;
            MissileState next = GuidedMissileRule.Advance(state, steerPoint, flySpeed, turnDegreesPerSecond, deltaTime, SlowAt);
            if (Sweep(Physics.defaultPhysicsScene, state.Position, next.Position, wallRadius, stickRadius, Owner.ActorNumber, Owner.TeamId, IsShielded,
                      out MissileContact contact, out Vector3 at, out IDamageable target))
            {
                state = new MissileState(at, next.Heading);
                body.Place(state);
                if (contact == MissileContact.Sticks)
                    StickTo(target);
                else
                    EndFlight(contact == MissileContact.Blocked ? MissileEnd.Blocked : MissileEnd.Wall);
                return;
            }

            state = next;
            body.Place(state);
            if (Time.time - startedAt >= flightSeconds || !ArenaSymmetry.IsInsideArena(state.Position, 0f))
            {
                EndFlight(MissileEnd.TimeUp);
                return;
            }

            ghost = GuidedMissileRule.Advance(ghost, ghostPoint, flySpeed, turnDegreesPerSecond, deltaTime, SlowAt);
            int side = GuidedMissileRule.TurnBackSide(state, steerPoint);
            if (GuidedMissileRule.SteerDue(Time.time - sentAt, state, ghost, hullChanged, side != 0 && side != sentSide))
            {
                SendPhase(PhaseSteer, new CastPayload { Origin = state.Position, Direction = WeakSpotRule.Along(state.Heading), Point = steerPoint,
                                                        Seed = flight, FloatArg = HullLeft });
                PhotonNetwork.SendAllOutgoingCommands(); // now, not at the next send tick: the others' copy is wrong for exactly this long
                NoteSent();
            }
        }

        private void NoteSent()
        {
            ghost = state;
            ghostPoint = steerPoint;
            sentAt = Time.time;
            sentSide = GuidedMissileRule.TurnBackSide(state, steerPoint);
            hullChanged = false;
        }

        public float HullLeft => hull != null ? hitPoints - hull.DamageAbsorbed : hitPoints;

        /// <summary>A gun's hit on the missile, as the machine that flies it sees it (GuidedMissileBody).</summary>
        internal void TakeHullHit(in DamageInfo info)
        {
            if (!Driving || hull == null || hull.ApplyDamage(info.Amount, info.Source) <= 0f)
                return;
            hullChanged = true;
            body.ShowHull(HullLeft / hitPoints);
            if (hull.Destroyed)
                EndFlight(MissileEnd.ShotDown);
        }

        private void StickTo(IDamageable target)
        {
            struck = target;
            PhotonView victim = (target as Component).GetComponentInParent<PhotonView>(); // none on a practice dummy
            Stuck++;
            SendPhase(PhaseStuck, new CastPayload { Origin = state.Position, IntArg = victim != null ? victim.OwnerActorNr : -1, Seed = flight,
                                                    FloatArg = WeakSpotRule.SideFrom(WeakSpotRule.Along(state.Heading)) });
            struck = null;
            if (victim != null)
                RespawnShield.NoteMyEffectOnCopy(victim, Owner.ActorNumber); // marking an enemy ends his own respawn bubble, like any effect on one
        }

        private void EndFlight(MissileEnd reason)
        {
            Ended[(int)reason]++;
            SendPhase(PhaseEnded, new CastPayload { Origin = state.Position, IntArg = (int)reason, Seed = flight });
        }

        private static bool IsShielded(IDamageable target)
        {
            PhotonView view = (target as Component).GetComponentInParent<PhotonView>();
            return (view != null && RespawnShield.IsUpFor(view.Owner)) || (target is PlayerHealth health && health.ShowsImmuneLook);
        }

        /// <summary>The first thing the missile touches flying from one point to the next that it does not pass: a wall or Cover with its thin body, an
        /// enemy within Stick Radius that no wall hides from it.</summary>
        internal static bool Sweep(PhysicsScene physics, Vector3 from, Vector3 to, float wallRadius, float stickRadius, int ownerActor, int ownerTeam,
                                   Func<IDamageable, bool> shielded, out MissileContact contact, out Vector3 at, out IDamageable target)
        {
            contact = MissileContact.PassesThrough;
            at = to;
            target = null;
            Vector3 leg = to - from;
            float length = leg.magnitude;
            if (length < 1e-5f)
                return false;
            Vector3 along = leg / length;
            int building = LayerMask.GetMask("Building"), solid = building | LayerMask.GetMask("Default");
            float nearest = float.MaxValue;

            int count = physics.SphereCast(from, wallRadius, along, Hits, length, solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance >= nearest || IsBody(hit.collider.GetComponentInParent<IDamageable>()))
                    continue;
                // Launched right beside a wall it already touches it: only flying into it ends the flight, not flying along or away.
                if (hit.distance <= 0f && !hit.collider.Raycast(new Ray(from, along), out _, length + wallRadius))
                    continue;
                nearest = hit.distance;
                contact = MissileContact.Wall;
            }

            count = physics.SphereCast(from, stickRadius, along, Hits, length, solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                IDamageable found = hit.collider.GetComponentInParent<IDamageable>();
                if (!IsBody(found) || hit.distance > nearest)
                    continue;
                MissileContact met = GuidedMissileRule.Contact(true, found.IsAlive, ownerActor, ownerTeam, found.ActorNumber, found.TeamId,
                                                               shielded != null && shielded(found));
                if (met == MissileContact.PassesThrough)
                    continue;
                Vector3 here = from + along * hit.distance, middle = hit.collider.bounds.center;
                middle.y = here.y;
                Vector3 across = middle - here;
                if (across.sqrMagnitude > 1e-6f && physics.Raycast(here, across.normalized, across.magnitude, building, QueryTriggerInteraction.Ignore))
                    continue;
                nearest = hit.distance;
                contact = met;
                target = found;
            }

            if (contact == MissileContact.PassesThrough)
                return false;
            at = from + along * nearest;
            return true;
        }

        private static bool IsBody(IDamageable found) => found != null && !(found is IStructure);

        // ---- every client -------------------------------------------------------------------------

        // Update, not LateUpdate: TeamSight takes this frame's eyes in its own LateUpdate.
        private void Update()
        {
            if (body == null)
                return;
            if (Driving)
                Drive(Time.deltaTime);
            else
                Follow(Time.deltaTime);
        }

        /// <summary>Another client's copy: the same flight from the last steer heard. It decides nothing.</summary>
        private void Follow(float deltaTime)
        {
            if (Time.time - heardAt > SilenceSeconds)
            {
                // Not noted as ended: if it was only a hiccup, the next steer brings it back.
                EndHere(false, MissileEnd.TimeUp, false);
                return;
            }
            if (atWall)
                return;

            MissileState next = GuidedMissileRule.Advance(state, steerPoint, flySpeed, turnDegreesPerSecond, deltaTime, SlowAt);
            if (Sweep(Physics.defaultPhysicsScene, state.Position, next.Position, wallRadius, stickRadius, Owner.ActorNumber, Owner.TeamId, IsShielded,
                      out MissileContact contact, out Vector3 at, out _))
            {
                if (contact == MissileContact.Wall)
                {
                    next.Position = at;
                    atWall = true;
                }
                else if (Time.time > heldUntil + SilenceSeconds)
                {
                    heldUntil = Time.time + TouchHoldSeconds;
                    heldAt = at;
                }
            }
            state = next;
            body.Place(Time.time < heldUntil ? new MissileState(heldAt, state.Heading) : state);
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            int number = cast.Payload.Seed;
            switch (cast.Phase)
            {
                case PhaseLaunch:
                    Begin(cast, hitPoints, true);
                    return;
                case PhaseSteer:
                    if (Driving)
                        return;
                    if (GuidedMissileRule.IgnoresSteer(number, lastEnded))
                        return;
                    if (body == null)
                        Begin(cast, cast.Payload.FloatArg, false); // joined mid-flight, or a hiccup ended this copy early
                    else
                        HearSteer(cast);
                    return;
                case PhaseStuck:
                    EndHere(true, MissileEnd.TimeUp, true);
                    lastEnded = number;
                    OpenWeakSpot(cast);
                    return;
                case PhaseEnded:
                    EndHere(false, (MissileEnd)cast.Payload.IntArg, true);
                    lastEnded = number;
                    return;
            }
        }

        private static float Late(in CastEvent cast) => Mathf.Clamp(cast.SecondsLate, 0f, MaxSecondsLate);

        private MissileState CaughtUp(in CastEvent cast) =>
            GuidedMissileRule.Advance(new MissileState(cast.Payload.Origin, WeakSpotRule.Bearing(cast.Payload.Direction)), cast.Payload.Point,
                                      flySpeed, turnDegreesPerSecond, Late(cast), SlowAt);

        private void Begin(in CastEvent cast, float hullLeft, bool launchedNow)
        {
            if (body != null)
                EndHere(false, MissileEnd.Cancelled, true);
            flight = cast.Payload.Seed;
            lastEnded = -1;
            Driving = cast.IsCasterClient;
            steerPoint = cast.Payload.Point;
            state = CaughtUp(cast);
            startedAt = heardAt = Time.time;
            atWall = false;
            heldUntil = float.NegativeInfinity;
            hull = new CoverDamageState(hitPoints);
            body = GuidedMissileBody.Begin(this, Theme, Definition.Id, cast.CasterActor, cast.CasterTeam, state, targetRadius, sightShare, launchedNow);
            body.ShowHull(hullLeft / hitPoints);
            NoteSent();
        }

        private void HearSteer(in CastEvent cast)
        {
            steerPoint = cast.Payload.Point;
            state = CaughtUp(cast);
            heardAt = Time.time;
            atWall = false;
            if (Time.time >= heldUntil)
                body.Correct(state);
            body.ShowHull(cast.Payload.FloatArg / hitPoints);
        }

        private void EndHere(bool stuck, MissileEnd reason, bool remember)
        {
            Driving = false;
            if (body == null)
                return;
            if (remember)
                lastEnded = flight;
            body.Finish(stuck, reason, false);
            body = null;
        }

        private void OpenWeakSpot(in CastEvent cast)
        {
            GameObject marked = null;
            if (cast.Payload.IntArg >= 0)
            {
                PhotonView victim = PlayerLookup.GetPhotonViewFor(cast.Payload.IntArg);
                PlayerHealth health = victim != null ? victim.GetComponent<PlayerHealth>() : null;
                if (health != null && health.IsAlive)
                    marked = victim.gameObject;
            }
            else if (struck is Component dummy)
            {
                marked = dummy.gameObject; // a practice dummy is not networked: only Charlie's own screen marks it
            }
            if (marked == null)
                return;
            float left = weakSpotSeconds - Mathf.Clamp(cast.SecondsLate, 0f, weakSpotSeconds);
            WeakSpot.Ensure(marked).Open(cast.Payload.FloatArg, weakSpotDegrees, weakSpotBonus, left, cast.CasterActor, cast.CasterTeam, Theme,
                                         Definition.Id, () => BonusHits++);
        }

        /// <summary>His death and a kit change reach every client; a round start only his own, so he tells the others. A stun, a silence or being held
        /// to the ground do not stop a missile already in the air.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (body == null || (reason != InterruptReason.Died && reason != InterruptReason.Unequipped))
                return;
            if (Driving)
                EndFlight(MissileEnd.Cancelled);
            EndHere(false, MissileEnd.Cancelled, true); // when the message could not go out, and on every other client
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Flies {ShopNumberFormat.Compact(flightSeconds)}s at {ShopNumberFormat.Compact(flySpeed)} m/s toward your cursor, {ShopNumberFormat.Compact(hitPoints)} HP",
                                   $"Weak spot: {ShopNumberFormat.Compact(weakSpotDegrees)}° for {ShopNumberFormat.Compact(weakSpotSeconds)}s, your team's shots through it +{ShopNumberFormat.Compact(weakSpotBonus * 100f)}%");
    }
}
