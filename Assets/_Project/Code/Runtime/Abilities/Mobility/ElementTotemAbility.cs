using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;

namespace Overpower.Abilities
{
    /// <summary>
    /// Totem Tommy's Shift: the first press starts a shuffle through Fire, Earth and Ice; right click (TakesPressOf, instead of the air
    /// totem) or the shuffle running out stops it on the element showing, and right click again starts it cycling again from there; the
    /// next press places that element's totem at the cursor (tossed beyond Toss Beyond), which costs the cooldown. A press during the
    /// shuffle places the element showing at once.
    /// WHO DECIDES: the caster's client starts, stops, restarts and places; the start and restart carry the first element, the stop and the
    /// place carry the element, so every client shows the same. Every client runs the placed totem itself (ElementTotem). Moves nobody.
    /// </summary>
    public sealed class ElementTotemAbility : AbilityModule, ISlotIcon
    {
        private const byte PhaseStopped = 1;
        private const byte PhaseRestarted = 2;
        private const int ActionStart = 0;
        private const int ActionPlace = 1;

        // Not a design number: how far back toward Tobias a spot outside the arena is tried again.
        private const float SearchStep = 0.25f;

        // Not a design number: the floor probe looks this far above the chosen spot.
        private const float FloorProbeUp = 1.5f;

        [Header("Shuffle")]
        [SerializeField, Min(0.05f), Tooltip("How long each element shows during the shuffle, in seconds: shorter is harder to stop on the one you want.")]
        private float shuffleStepSeconds = 0.6f;

        [SerializeField, Min(0.1f), Tooltip("How long the shuffle runs before it stops by itself on the element showing, in seconds.")]
        private float shuffleMaxSeconds = 6f;

        [Header("Placing")]
        [SerializeField, Min(0f), Tooltip("How far from Tommy the totem can be put, in metres; the cursor further away puts it this far.")]
        private float maxToss = 10f;

        [SerializeField, Min(0f), Tooltip("Beyond this many metres the totem is thrown in an arc to the cursor; closer, he sets it down.")]
        private float tossBeyond = 2f;

        [SerializeField, Min(0.1f), Tooltip("How long the totem stands, in seconds.")]
        private float lastsSeconds = 6f;

        [Header("Fire")]
        [SerializeField, Min(0f), Tooltip("Damage a second to every enemy near the Fire totem.")]
        private float fireDamagePerSecond = 8f;

        [SerializeField, Min(0.1f), Tooltip("How far the Fire totem burns, in metres (radius): the ring on the floor.")]
        private float fireRadius = 3.5f;

        [Header("Earth")]
        [SerializeField, Range(0f, 1f), Tooltip("How much slower enemies near the Earth totem move: 0.2 is 20% slower. It goes half a second after they step out.")]
        private float earthSlow = 0.2f;

        [SerializeField, Min(0.1f), Tooltip("How far the Earth totem slows, in metres (radius).")]
        private float earthRadius = 4f;

        [Header("Ice")]
        [SerializeField, Min(0.1f), Tooltip("How often the Ice totem gives the allies near it (Tommy too) one more barrier charge, in seconds; the first at once.")]
        private float icePulseSeconds = 2.5f;

        [SerializeField, Min(0.1f), Tooltip("How far the Ice totem reaches, in metres (radius).")]
        private float iceRadius = 4f;

        [SerializeField, Range(0f, 1f), Tooltip("How much less a hit on a barrier's wearer deals, for each charge: 0.35 is 35% less. Each hit uses up " +
                 "one charge; a burn or a zone's tick does not use one.")]
        private float iceBarrierShare = 0.35f;

        [SerializeField, Min(1), Tooltip("How many barrier charges one Ice totem gives each ally over its whole life, one per pulse while they stand near it. " +
                 "Used charges do not come back from the same totem.")]
        private int iceBarrierCharges = 3;

        [SerializeField, Min(0.1f), Tooltip("How long the charges wait for a hit before they melt, in seconds; every pulse starts the time again for " +
                 "all of them. A little longer than the pulse, so an ally who stays near the totem keeps them.")]
        private float iceBarrierSeconds = 3f;

        [SerializeField, Min(0f), Tooltip("How long the charges last after the Ice totem is gone, in seconds: the totem's last pulse keeps an " +
                 "ally's charges until this long past its end.")]
        private float iceAfterSeconds = 3f;

        [Header("HUD")]
        [SerializeField, Tooltip("The Shift slot's icon while the shuffle shows Fire (or Fire waits to be placed).")]
        private Sprite fireIcon;

        [SerializeField, Tooltip("The Shift slot's icon while the shuffle shows Earth.")]
        private Sprite earthIcon;

        [SerializeField, Tooltip("The Shift slot's icon while the shuffle shows Ice.")]
        private Sprite iceIcon;

        // Every client: the shuffle as the caster's messages describe it.
        private readonly ElementShuffle shuffle = new ElementShuffle();
        private ElementGlyphView glyph;

        public ShufflePhase Phase => shuffle.Phase;

        /// <summary>The element the shuffle shows now (or the one waiting to be placed); None while idle.</summary>
        public TotemElement ShowingElement => shuffle.Showing(Time.time, shuffleStepSeconds, shuffleMaxSeconds);

        public float ShuffleStepSeconds => shuffleStepSeconds;
        public float ShuffleMaxSeconds => shuffleMaxSeconds;
        public float MaxToss => maxToss;
        public float LastsSeconds => lastsSeconds;

        public TotemAura Aura => new TotemAura
        {
            FireDamagePerSecond = fireDamagePerSecond, FireRadius = fireRadius,
            EarthSlow = earthSlow, EarthRadius = earthRadius,
            IcePulseSeconds = icePulseSeconds, IceRadius = iceRadius, IceShare = iceBarrierShare, IceSeconds = iceBarrierSeconds,
            IceCharges = iceBarrierCharges, IceAfterSeconds = iceAfterSeconds,
        };

        /// <summary>The slot glows while the shuffle runs and while a chosen element waits to be placed.</summary>
        public override bool IsActive => shuffle.Phase != ShufflePhase.Idle;

        public Sprite SlotIcon
        {
            get
            {
                switch (ShowingElement)
                {
                    case TotemElement.Fire: return fireIcon;
                    case TotemElement.Earth: return earthIcon;
                    case TotemElement.Ice: return iceIcon;
                    default: return null;
                }
            }
        }

        // The cooldown starts when the totem is placed, not when the shuffle starts.
        protected override bool SpendsChargeOnCast => false;

        public override void OnEquip()
        {
            glyph = ElementGlyphView.Create(this, Owner.Weapon, Owner.PhotonView, Owner.Health != null ? Owner.Health.Theme : null);
        }

        private void OnDestroy()
        {
            if (glyph != null)
                Destroy(glyph.gameObject);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            if (shuffle.Phase == ShufflePhase.Idle)
            {
                payload = new CastPayload { Origin = ctx.Origin, IntArg = ActionStart, Seed = ElementShuffle.StartIndexFromSeed(Random.Range(0, 3)) };
                return true;
            }

            TotemElement element = ShowingElement;
            if (element == TotemElement.None || !SpendCharge())
            {
                payload = default;
                return false;
            }
            payload = new CastPayload
            {
                Origin = ctx.Origin,
                Point = TotemSpot(ctx.Origin, ctx.TargetPoint),
                IntArg = ActionPlace,
                Seed = (int)element,
            };
            return true;
        }

        public override bool TakesPressOf(Data.AbilitySlot slot)
        {
            if (slot != Data.AbilitySlot.Attachment)
                return false;
            switch (ElementShuffle.OnRightClick(shuffle.Phase))
            {
                case ShuffleClick.Stop:
                    SendStop(shuffle.Stop(Time.time, shuffleStepSeconds, shuffleMaxSeconds));
                    return true;
                case ShuffleClick.Restart:
                    int from = (int)ShowingElement;
                    shuffle.Start(from, Time.time);
                    SendPhase(PhaseRestarted, new CastPayload { Seed = from });
                    return true;
                default:
                    return false;
            }
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (shuffle.RunsOut(Time.time, shuffleMaxSeconds))
                SendStop(shuffle.Stop(Time.time, shuffleStepSeconds, shuffleMaxSeconds));
        }

        private void SendStop(TotemElement element) => SendPhase(PhaseStopped, new CastPayload { IntArg = (int)element });

        internal override bool IsFollowUpCast(in CastPayload payload) => payload.IntArg == ActionPlace;

        /// <summary>The cursor's spot within Max Toss, walked back toward Tobias to the first spot inside the arena, on its floor.</summary>
        private Vector3 TotemSpot(Vector3 origin, Vector3 target)
        {
            Vector3 spot = TotemPlacementRule.ElementPoint(origin, target, maxToss);
            Vector3 toSpot = spot - origin;
            toSpot.y = 0f;
            float distance = toSpot.magnitude;
            Vector3 direction = distance > 0.0001f ? toSpot / distance : Vector3.zero;
            while (true)
            {
                Vector3 candidate = origin + direction * distance;
                if (ArenaSymmetry.IsInsideArena(candidate, 0f))
                {
                    candidate.y = GroundSnap.TryFindGroundY(candidate + Vector3.up * FloorProbeUp, out float floor) ? floor : origin.y;
                    return candidate;
                }
                if (distance <= 0f)
                    return origin;
                distance = Mathf.Max(0f, distance - SearchStep);
            }
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase == PhaseStopped)
            {
                shuffle.Choose((TotemElement)cast.Payload.IntArg);
                return;
            }
            if (cast.Phase == PhaseRestarted)
            {
                if (!cast.IsCasterClient)
                    shuffle.Start(cast.Payload.Seed, Time.time - cast.SecondsLate);
                return;
            }
            if (cast.Phase != 0)
                return;

            if (cast.Payload.IntArg == ActionStart)
            {
                shuffle.Start(cast.Payload.Seed, Time.time - cast.SecondsLate);
                return;
            }

            shuffle.Clear();
            var element = (TotemElement)cast.Payload.Seed;
            Vector3 hand = cast.Payload.Origin + Vector3.up;
            bool tossed = TotemPlacementRule.Tossed(cast.Payload.Origin, cast.Payload.Point, tossBeyond);
            int placedMs = PhotonNetwork.InRoom ? unchecked(PhotonNetwork.ServerTimestamp - Mathf.RoundToInt(cast.SecondsLate * 1000f)) : 0;
            ElementTotem.Place(Owner.Health != null ? Owner.Health.Theme : null, Definition.Id, cast.CasterActor, cast.CasterTeam, element,
                               cast.Payload.Point, hand, tossed, lastsSeconds - cast.SecondsLate, Aura, placedMs);
        }

        /// <summary>A death ends the shuffle and drops a chosen element on every client; a placed totem stands on. Swapped out (a new
        /// kit), his totem goes too.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;
            shuffle.Clear();
            if (reason == InterruptReason.Unequipped && Owner != null)
                ElementTotem.LiveFor(Owner.ActorNumber)?.Remove();
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Shuffle: a new element every {ShopNumberFormat.Compact(shuffleStepSeconds)}s, up to {ShopNumberFormat.Compact(shuffleMaxSeconds)}s",
                                   $"Totem up to {ShopNumberFormat.Compact(maxToss)}m away · stands {ShopNumberFormat.Compact(lastsSeconds)}s",
                                   $"Fire: {ShopNumberFormat.Compact(fireDamagePerSecond)} a second within {ShopNumberFormat.Compact(fireRadius)}m",
                                   $"Earth: enemies within {ShopNumberFormat.Compact(earthRadius)}m {ShopNumberFormat.Compact(earthSlow * 100f)}% slower",
                                   $"Ice: every {ShopNumberFormat.Compact(icePulseSeconds)}s allies within {ShopNumberFormat.Compact(iceRadius)}m gain a charge ({iceBarrierCharges} per totem): a hit {ShopNumberFormat.Compact(iceBarrierShare * 100f)}% less",
                                   $"Charges last {ShopNumberFormat.Compact(iceAfterSeconds)}s after the totem goes");
    }
}
