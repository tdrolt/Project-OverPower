using Photon.Pun;
using UnityEngine;
using UnityEngine.Serialization;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;

namespace Overpower.Abilities
{
    /// <summary>
    /// Totem Tommy's Shift: opens the element picker for Picker Seconds while he keeps walking. While it is open his four keys pick instead
    /// of their usual work: left click (his weapon fires as normal) cancels it, right click places Earth, Shift Fire and Space Water, each
    /// at the cursor (tossed beyond Toss Beyond). A placement costs the cooldown; a cancel or the time running out costs nothing. His air
    /// totem and his ultimate cannot be cast while it is open (TakesPressOf takes their presses).
    /// WHO DECIDES: only the caster's client runs and shows the picker (the open message reaches the others, which ignore it); a placement
    /// carries the element, so every client puts the same totem. Every client runs the placed totem itself (ElementTotem). Moves nobody.
    /// </summary>
    public sealed class ElementTotemAbility : AbilityModule, ISlotPicker
    {
        private const byte PhasePlaced = 1;
        private const int ActionOpen = 0;
        private const int ActionPlace = 1;

        // Not a design number: how far back toward Tobias a spot outside the arena is tried again.
        private const float SearchStep = 0.25f;

        // Not a design number: the floor probe looks this far above the chosen spot.
        private const float FloorProbeUp = 1.5f;

        [Header("Picker")]
        [SerializeField, Min(0.1f), Tooltip("How long the element picker stays open after Shift, in seconds, before it closes by itself with nothing placed and no cooldown spent.")]
        private float pickerSeconds = 5f;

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

        [Header("Water")]
        [SerializeField, Min(0.1f), Tooltip("How often the Water totem gives the allies near it (Tommy too) one more barrier charge, in seconds; the first at once.")]
        private float icePulseSeconds = 2.5f;

        [SerializeField, Min(0.1f), Tooltip("How far the Water totem reaches, in metres (radius).")]
        private float iceRadius = 4f;

        [SerializeField, Range(0f, 1f), Tooltip("How much less a hit on a barrier's wearer deals, for each charge: 0.35 is 35% less. Each hit uses up " +
                 "one charge; a burn or a zone's tick does not use one.")]
        private float iceBarrierShare = 0.35f;

        [SerializeField, Min(1), Tooltip("How many barrier charges one Water totem gives each ally over its whole life, one per pulse while they stand near it. " +
                 "Used charges do not come back from the same totem.")]
        private int iceBarrierCharges = 3;

        [SerializeField, Min(0.1f), Tooltip("How long the charges wait for a hit before they melt, in seconds; every pulse starts the time again for " +
                 "all of them. A little longer than the pulse, so an ally who stays near the totem keeps them.")]
        private float iceBarrierSeconds = 3f;

        [SerializeField, Min(0f), Tooltip("How long the charges last after the Water totem is gone, in seconds: the totem's last pulse keeps an " +
                 "ally's charges until this long past its end.")]
        private float iceAfterSeconds = 3f;

        [Header("HUD")]
        [SerializeField, Tooltip("The Shift square's icon in the picker: Fire.")]
        private Sprite fireIcon;

        [SerializeField, Tooltip("The right-click square's icon in the picker: Earth.")]
        private Sprite earthIcon;

        [SerializeField, FormerlySerializedAs("iceIcon"), Tooltip("The Space square's icon in the picker: Water.")]
        private Sprite waterIcon;

        // Owner only.
        private readonly ElementPicker picker = new ElementPicker();
        private PlayerInputRouter input;
        private ElementGlyphView glyph;

        public float PickerSeconds => pickerSeconds;
        public float MaxToss => maxToss;
        public float LastsSeconds => lastsSeconds;

        public TotemAura Aura => new TotemAura
        {
            FireDamagePerSecond = fireDamagePerSecond, FireRadius = fireRadius,
            EarthSlow = earthSlow, EarthRadius = earthRadius,
            IcePulseSeconds = icePulseSeconds, IceRadius = iceRadius, IceShare = iceBarrierShare, IceSeconds = iceBarrierSeconds,
            IceCharges = iceBarrierCharges, IceAfterSeconds = iceAfterSeconds,
        };

        public bool PickerOpen => picker.IsOpen(Time.time, pickerSeconds);
        public float PickerTimeLeft01 => picker.TimeLeft01(Time.time, pickerSeconds);

        /// <summary>The slot glows while the picker is open.</summary>
        public override bool IsActive => PickerOpen;

        public PickerSquare SquareFor(PickerKey key)
        {
            ArenaLook look = Owner != null && Owner.Health != null && Owner.Health.Theme != null ? Owner.Health.Theme.arenaLook : null;
            switch (key)
            {
                case PickerKey.RightClick: return new PickerSquare("Earth", earthIcon, TotemLook.ColourOf(look, TotemElement.Earth));
                case PickerKey.Shift: return new PickerSquare("Fire", fireIcon, TotemLook.ColourOf(look, TotemElement.Fire));
                case PickerKey.Space: return new PickerSquare("Water", waterIcon, TotemLook.ColourOf(look, TotemElement.Ice));
                default: return new PickerSquare("Cancel", null, Color.white);
            }
        }

        // The cooldown starts when the totem is placed, not when the picker opens.
        protected override bool SpendsChargeOnCast => false;

        public override void OnEquip()
        {
            glyph = ElementGlyphView.Create(Owner.Weapon, Owner.PhotonView, Owner.Health != null ? Owner.Health.Theme : null);
            if (Owner.IsMine)
            {
                input = Owner.Root.GetComponent<PlayerInputRouter>();
                if (input != null)
                    input.PrimaryPressed += HandleShootPressed;
            }
        }

        private void OnDestroy()
        {
            if (input != null)
                input.PrimaryPressed -= HandleShootPressed;
            if (glyph != null)
                Destroy(glyph.gameObject);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            if (!PickerOpen)
            {
                payload = new CastPayload { Origin = ctx.Origin, IntArg = ActionOpen };
                return true;
            }
            return TryBuildPlacement(PickerKey.Shift, ctx, out payload);
        }

        /// <summary>His weapon fires as normal on the same click; the picker closes with nothing placed.</summary>
        private void HandleShootPressed() => picker.Press(PickerKey.Shoot, Time.time, pickerSeconds);

        /// <summary>While the picker is open, right click and Space pick instead of casting the air totem and the ultimate.</summary>
        public override bool TakesPressOf(Data.AbilitySlot slot)
        {
            PickerKey key;
            if (slot == Data.AbilitySlot.Attachment)
                key = PickerKey.RightClick;
            else if (slot == Data.AbilitySlot.Ultimate)
                key = PickerKey.Space;
            else
                return false;
            if (!PickerOpen)
                return false;

            if (TryBuildPlacement(key, CurrentContext(), out CastPayload payload))
                SendPhase(PhasePlaced, payload);
            return true;
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (picker.TimedOut(Time.time, pickerSeconds))
                picker.Close();
        }

        private bool TryBuildPlacement(PickerKey key, in CastContext ctx, out CastPayload payload)
        {
            TotemElement element = picker.Press(key, Time.time, pickerSeconds);
            if (!ElementPicker.SpendsCooldown(element) || !SpendCharge())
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
            if (cast.Phase == 0 && cast.Payload.IntArg == ActionOpen)
            {
                if (cast.IsCasterClient)
                {
                    picker.Open(Time.time - cast.SecondsLate);
                    PlayOpenSound();
                }
                return;
            }
            if (cast.Phase != 0 && cast.Phase != PhasePlaced)
                return;

            picker.Close();
            var element = (TotemElement)cast.Payload.Seed;
            Vector3 hand = cast.Payload.Origin + Vector3.up;
            bool tossed = TotemPlacementRule.Tossed(cast.Payload.Origin, cast.Payload.Point, tossBeyond);
            int placedMs = PhotonNetwork.InRoom ? unchecked(PhotonNetwork.ServerTimestamp - Mathf.RoundToInt(cast.SecondsLate * 1000f)) : 0;
            ElementTotem.Place(Owner.Health != null ? Owner.Health.Theme : null, Definition.Id, cast.CasterActor, cast.CasterTeam, element,
                               cast.Payload.Point, hand, tossed, lastsSeconds - cast.SecondsLate, Aura, placedMs);
        }

        private void PlayOpenSound()
        {
            ArenaLook look = Owner.Health != null && Owner.Health.Theme != null ? Owner.Health.Theme.arenaLook : null;
            if (look != null && look.pickerOpenSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.pickerOpenSound, transform.position);
        }

        /// <summary>A death closes the picker; a placed totem stands on. Swapped out (a new kit), his totem goes too.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;
            picker.Close();
            if (reason == InterruptReason.Unequipped && Owner != null)
                ElementTotem.LiveFor(Owner.ActorNumber)?.Remove();
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Shift opens a picker for {ShopNumberFormat.Compact(pickerSeconds)}s: right click Earth, Shift Fire, Space Water, left click cancels",
                                   $"Totem up to {ShopNumberFormat.Compact(maxToss)}m away · stands {ShopNumberFormat.Compact(lastsSeconds)}s",
                                   $"Fire: {ShopNumberFormat.Compact(fireDamagePerSecond)} a second within {ShopNumberFormat.Compact(fireRadius)}m",
                                   $"Earth: enemies within {ShopNumberFormat.Compact(earthRadius)}m {ShopNumberFormat.Compact(earthSlow * 100f)}% slower",
                                   $"Water: every {ShopNumberFormat.Compact(icePulseSeconds)}s allies within {ShopNumberFormat.Compact(iceRadius)}m gain a charge ({iceBarrierCharges} per totem): a hit {ShopNumberFormat.Compact(iceBarrierShare * 100f)}% less",
                                   $"Charges last {ShopNumberFormat.Compact(iceAfterSeconds)}s after the totem goes");
    }
}
