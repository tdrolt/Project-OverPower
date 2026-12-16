using UnityEngine;
using UnityEngine.Rendering;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// Bruno's Cover: right click shows a hologram of the wall at the aim (at most Range Share of his gun's range away); Space turns it Turn
    /// Degrees to the right, Shift to the left; right click again places it; left click (his gun fires as normal) cancels with nothing spent,
    /// and so does the placement running out of time. The bar under him shows the four keys (ISlotPicker). The wall blocks projectiles and
    /// movement in both directions, its owner's included; what it does once it stands lives on CoverWall.
    /// WHO DECIDES: only the caster's client shows the hologram and decides the spot; the placement cast carries the point and the facing,
    /// and only the caster's machine spawns the networked wall. The placement check is one Physics.CheckBox facing the wall's way.
    /// </summary>
    public sealed class DeployableCoverAbility : AbilityModule, ISlotPicker
    {
        [SerializeField, Tooltip("The wall that gets placed - a networked object that must live in " +
                 "Assets/_Project/Design/Resources (PhotonNetwork.Instantiate resolves it by name). Its own Width, " +
                 "Height, Thickness and Hit Points are the single home for those numbers; this " +
                 "ability only reads its size to validate a placement and its name to spawn it.")]
        private GameObject coverPrefab;

        [SerializeField, Tooltip("The nearest the wall can go, in metres from him: aiming closer puts it this far out along the aim.")]
        private float placementDistance = 3f;

        [SerializeField, Range(0.1f, 1f), Tooltip("The farthest the wall can go: this share of his gun's range (0.7 = 70%).")]
        private float rangeShareOfWeapon = 0.7f;

        [SerializeField, Min(1f), Tooltip("How far one press of Space (right) or Shift (left) turns the wall, in degrees.")]
        private float turnDegrees = 30f;

        [SerializeField, Min(0.5f), Tooltip("How long the hologram stays up waiting for the second right click, in seconds; then it goes with nothing spent.")]
        private float placeSeconds = 6f;

        [SerializeField, Tooltip("The bar's picture for Place (right click). Empty = the ability's own icon.")]
        private Sprite placeIcon;

        // Owner only: the prefab's own CoverWall, read once so the placement check and the spawn agree on the same size.
        private CoverWall coverTemplate;
        private bool placing;
        private float placingSince;
        private int turnSteps;
        private PlayerInputRouter input;
        private GameObject hologram;
        private Material hologramMaterial;
        private Color hologramColour;

        public bool PickerOpen => placing && Time.time - placingSince < placeSeconds;
        public float PickerTimeLeft01 => placing ? Mathf.Clamp01(1f - (Time.time - placingSince) / placeSeconds) : 0f;
        public override bool IsActive => PickerOpen;
        /// <summary>The bot's way to angle the wall: how many turns (positive = right) the hologram has now.</summary>
        public int TurnSteps => turnSteps;

        public override void OnEquip()
        {
            coverTemplate = coverPrefab != null ? coverPrefab.GetComponent<CoverWall>() : null;

            if (coverPrefab == null)
                Debug.LogError($"[DeployableCoverAbility] {name}: Cover Prefab is not assigned - cover cannot be placed.");
            else if (coverTemplate == null)
                Debug.LogError($"[DeployableCoverAbility] {name}: Cover Prefab '{coverPrefab.name}' has no CoverWall component.");

            if (Owner.IsMine)
            {
                input = Owner.Root.GetComponent<PlayerInputRouter>();
                if (input != null)
                    input.PrimaryPressed += Cancel;
            }
        }

        private void OnDestroy()
        {
            if (input != null)
                input.PrimaryPressed -= Cancel;
            HideHologram();
            if (hologramMaterial != null)
                Destroy(hologramMaterial);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            placementDistance = Mathf.Max(0f, placementDistance);
        }

        public PickerSquare SquareFor(PickerKey key)
        {
            Color glow = Owner != null && Owner.Health != null && Owner.Health.Theme != null ? Owner.Health.Theme.slotActiveGlowColor : Color.white;
            switch (key)
            {
                // Words, not arrows: the HUD font has no turn arrows.
                case PickerKey.Space: return new PickerSquare(turnDegrees.ToString("0") + "° right", null, glow);
                case PickerKey.Shift: return new PickerSquare(turnDegrees.ToString("0") + "° left", null, glow);
                case PickerKey.RightClick: return new PickerSquare("Place", placeIcon != null ? placeIcon : Definition != null ? Definition.Icon : null, glow);
                default: return new PickerSquare("Cancel", null, Color.white);
            }
        }

        // ---- owner only ---------------------------------------------------------------------------

        /// <summary>The first right click shows the hologram (nothing is sent or spent); the second places the wall where it shows.</summary>
        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (coverTemplate == null)
                return false; // OnEquip already logged why.

            if (!PickerOpen)
            {
                placing = true;
                placingSince = Time.time;
                turnSteps = 0;
                return false;
            }

            Place(ctx, out Vector3 point, out Vector3 facing);
            if (IsBlocked(point, facing))
                return false; // Refused, nothing spent; the hologram stays up.

            placing = false;
            HideHologram();
            payload = new CastPayload { Origin = ctx.Origin, Direction = facing, Point = point };
            return true;
        }

        /// <summary>While the hologram is up, Space and Shift turn it instead of casting the ultimate or the Shift ability.</summary>
        public override bool TakesPressOf(Data.AbilitySlot slot)
        {
            if (!PickerOpen)
                return false;
            if (slot == Data.AbilitySlot.Ultimate) { turnSteps++; return true; }
            if (slot == Data.AbilitySlot.Mobility) { turnSteps--; return true; }
            return false;
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (placing && (!PickerOpen || !canAct))
                Cancel();
            if (!PickerOpen)
            {
                HideHologram();
                return;
            }
            Place(CurrentContext(), out Vector3 point, out Vector3 facing);
            ShowHologram(point, facing, !IsBlocked(point, facing));
        }

        public override void Interrupt(InterruptReason reason) => Cancel();

        private void Cancel()
        {
            placing = false;
            HideHologram();
        }

        private void Place(in CastContext ctx, out Vector3 point, out Vector3 facing)
        {
            float range = Owner.Weapon != null && Owner.Weapon.Weapon != null ? Owner.Weapon.Weapon.MaxRange : placementDistance;
            float max = CoverPlacementRule.MaxMetres(range, rangeShareOfWeapon, placementDistance);
            point = CoverPlacementRule.Point(ctx.Origin, ctx.TargetPoint, ctx.AimDirection, placementDistance, max);
            facing = CoverPlacementRule.Facing(ctx.AimDirection, turnSteps, turnDegrees);
        }

        // ---- the hologram (caster's own screen) ---------------------------------------------------

        private void ShowHologram(Vector3 point, Vector3 facing, bool placeable)
        {
            if (hologram == null && !BuildHologram())
                return;
            hologram.transform.SetPositionAndRotation(point + Vector3.up * (CoverWall.GroundLift + coverTemplate.Height * 0.5f),
                                                      Quaternion.LookRotation(facing, Vector3.up));
            Color colour = placeable ? hologramColour : new Color(0.9f, 0.25f, 0.2f, hologramColour.a);
            RespawnBubbleLook.Dress(hologramMaterial, Owner.Health.Theme.arenaLook, colour, Owner.ActorNumber);
            if (!hologram.activeSelf)
                hologram.SetActive(true);
        }

        private bool BuildHologram()
        {
            UiTheme theme = Owner.Health != null ? Owner.Health.Theme : null;
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.hologram == null)
                return false;
            hologram = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hologram.name = "Cover Hologram";
            Destroy(hologram.GetComponent<Collider>());
            hologram.transform.localScale = new Vector3(coverTemplate.Width, coverTemplate.Height, coverTemplate.Thickness);
            hologramMaterial = new Material(look.hologram) { name = "Cover Hologram (instance)" };
            hologramColour = LookColours.ForAbility(theme, Definition != null ? Definition.Id : -1, Owner.TeamId, LookFamily.Team);
            MeshRenderer renderer = hologram.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = hologramMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return true;
        }

        private void HideHologram()
        {
            if (hologram != null && hologram.activeSelf)
                hologram.SetActive(false);
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0 || !cast.IsCasterClient)
                return; // Only the caster's own machine ever places the real networked object.

            Quaternion rotation = Quaternion.LookRotation(cast.Payload.Direction, Vector3.up);
            NetworkedDeployable.Spawn(coverPrefab.name, cast.Payload.Point, rotation, null, Owner.ActorNumber, Owner.TeamId);
        }

        /// <summary>
        /// True if a wall-sized box at this point, facing direction, would overlap a wall, a barrier or a player's body
        /// (BodiesWallsAndBarriers: cover overlapping a barrier would leave part of the wall fused into it). Uses
        /// CoverWall.GroundLift, the exact lift the real collider is built with, so check volume and collider agree.
        /// </summary>
        private bool IsBlocked(Vector3 point, Vector3 direction)
        {
            float halfHeight = coverTemplate.Height * 0.5f;
            Vector3 center = point + new Vector3(0f, CoverWall.GroundLift + halfHeight, 0f);
            Vector3 halfExtents = new Vector3(coverTemplate.Width * 0.5f, halfHeight, coverTemplate.Thickness * 0.5f);
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);

            return Physics.CheckBox(center, halfExtents, rotation, ArenaLayers.BodiesWallsAndBarriers, QueryTriggerInteraction.Ignore);
        }

        public override string ShopStatsText()
        {
            CoverWall wall = coverPrefab != null ? coverPrefab.GetComponent<CoverWall>() : null;
            if (wall == null)
                return "";
            return ShopNumberFormat.Lines(
                $"Wall {ShopNumberFormat.Compact(wall.Width)}m wide, {ShopNumberFormat.Compact(wall.Height)}m tall",
                $"Right click to aim it, Space/Shift to turn it {ShopNumberFormat.Compact(turnDegrees)}°, right click to place",
                $"Absorbs {ShopNumberFormat.Compact(wall.HitPoints)} damage" + (wall.LifetimeSeconds > 0f ? $" · lasts {ShopNumberFormat.Compact(wall.LifetimeSeconds)}s" : ""));
        }
    }
}
